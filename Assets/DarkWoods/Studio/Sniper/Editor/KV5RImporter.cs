using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace DarkWoods.Studio.Editor
{
    [ScriptedImporter(3,"dwkv5r",400)]
    public sealed class KV5RImporter : ScriptedImporter
    {
        // 首次导入时先生成枪械预制体和共用的双臂骨架。
        static string[] GatherDependenciesFromSourceFile(string path) => new[]
        {
            "Assets/DarkWoods/Studio/KV2/Resources/StudioKV2.dwkv2",
            "Assets/DarkWoods/Studio/KV5R/KV5R.prefab",
            "Assets/DarkWoods/Studio/Sniper/KV5RGlass.shader"
        };

        const int Bolt=3;

        // The game prefab has one combined Bolt mesh. The narrow receiver
        // cover and its spur are stationary in the authored animation.
        static void SplitBolt(AssetImportContext ctx,KV2Rig rig,Transform prefab,MeshFilter part,
            Material paint,Vector3[] fixedPoints)
        {
            var source=part.sharedMesh;
            var vertices=source.vertices;
            var stationary=new bool[vertices.Length];
            var toGun=prefab.worldToLocalMatrix*part.transform.localToWorldMatrix;
            for(int i=0;i<vertices.Length;i++)
            {
                Vector3 point=toGun.MultiplyPoint3x4(vertices[i]);
                foreach(var p in fixedPoints)
                    if((point-p).sqrMagnitude<4e-12f){stationary[i]=true;break;}
            }
            var moving=new List<int>();
            var cover=new List<int>();
            var indices=source.triangles;
            for(int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                if(stationary[a]!=stationary[b] || stationary[b]!=stationary[c])
                    throw new InvalidDataException("KV5R 机匣盖与拉柄的几何已变动，请重采样");
                var dst=stationary[a]?cover:moving;
                dst.Add(a);dst.Add(b);dst.Add(c);
            }
            void Part(string name,int node,List<int> faces)
            {
                if(faces.Count==0)throw new InvalidDataException("KV5R 缺少 "+name);
                var mesh=Object.Instantiate(source);
                mesh.name=name;
                mesh.triangles=faces.ToArray();
                ctx.AddObjectToAsset(name,mesh);
                StudioGun.Attach(rig.nodes[node],prefab,part.transform,mesh,paint,"KV5R");
            }
            Part("Bolt",Bolt,moving);
            Part("Cover",KV2Rig.Gun,cover);
        }

        static void Lens(AssetImportContext ctx,KV2Rig rig,Vector3 center)
        {
            var lens=StudioGun.Child("KV5R_Optic",rig.nodes[KV2Rig.Gun]);
            lens.transform.localPosition=center;
            const float radius=.0195f;
            var mesh=new Mesh{name="KV5R · 39mm 目镜"};
            mesh.vertices=new[]{new Vector3(-radius,-radius),new Vector3(radius,-radius),
                new Vector3(-radius,radius),new Vector3(radius,radius)};
            mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};
            mesh.triangles=new[]{0,2,1,2,3,1};
            ctx.AddObjectToAsset("Optic",mesh);
            var mat=new Material(StudioGun.Read<Shader>(ctx,"Sniper/KV5RGlass.shader")){name="KV5R · 4×"};
            ctx.AddObjectToAsset("Glass",mat);
            lens.AddComponent<MeshFilter>().sharedMesh=mesh;
            rig.indicator=lens.AddComponent<MeshRenderer>();
            StudioGun.Finish(rig.indicator,mat);
            rig.indicator.enabled=false;
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            if(StudioGun.WaitingForPrefab(ctx,"KV5R"))return;
            using var r=new BinaryReader(File.OpenRead(ctx.assetPath));
            var model=StudioGun.Create(r,ctx,"KV5R","DWR1","Bolt",out var names);
            var (prefab,paint)=StudioGun.Load(ctx,model,"KV5R","Barrel/Brake/Muzzle");
            Vector3 Point()=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            int count=r.ReadInt32();
            if(count<=0 || count>512)throw new InvalidDataException("KV5R 机匣定位数据异常");
            var fixedPoints=new Vector3[count];
            for(int i=0;i<count;i++)fixedPoints[i]=Point();
            foreach(var part in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                string group=StudioGun.Group(part.transform,prefab);
                if(group=="Bolt"){SplitBolt(ctx,model,prefab,part,paint,fixedPoints);continue;}
                int driver=group switch
                {
                    "Magazine"=>KV2Rig.Magazine, "Trigger"=>KV2Rig.Trigger, _=>KV2Rig.Gun
                };
                StudioGun.Attach(model.nodes[driver],prefab,part.transform,part.sharedMesh,paint,"KV5R");
            }
            Lens(ctx,model,Point());
            model.clips=new[]{KV2Importer.ReadClip(r,ctx,names,"Actions","KV5R_",120)};
            if(r.BaseStream.Position!=r.BaseStream.Length || Mathf.Abs(model.clips[0].length-23.8f)>.0001f)
                throw new InvalidDataException("KV5R 动作长度不符");
            model.clips[0].SampleAnimation(model.gameObject,0);
            ctx.AddObjectToAsset("KV5R_06",model.gameObject);
            ctx.SetMainObject(model.gameObject);
        }
    }
}
