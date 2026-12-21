using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods.EditorTools
{
    // Blender 5.3 export in metres. The meshes are imported as subassets and referenced by
    // ordinary scene objects. No source file parsing or geometry building on the player.
    [ScriptedImporter(2,"tidekit")]
    public sealed class TideKitImporter : ScriptedImporter
    {
        static string Text(BinaryReader r)
        {
            int n=r.ReadInt32();
            if(n<0||n>2048)throw new InvalidDataException();
            return Encoding.UTF8.GetString(r.ReadBytes(n));
        }
        static Vector3 V(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var r=new BinaryReader(File.OpenRead(ctx.assetPath));
            if(r.ReadInt32()!=17)throw new InvalidDataException("Unknown harbour kit format");
            int count=r.ReadInt32();
            var root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));
            ctx.AddObjectToAsset("assembly",root);
            var ids=new System.Collections.Generic.Dictionary<string,int>();
            for(int i=0;i<count;++i)
            {
                string district=Text(r),name=Text(r);
                var item=new GameObject(district+"|"+name);
                item.transform.SetParent(root.transform,false);
                item.transform.localPosition=V(r);
                item.transform.localRotation=Quaternion.Euler(0,r.ReadSingle(),0);
                string key=item.name;
                ids.TryGetValue(key,out int number);
                ids[key]=number+1;
                if(number>0)item.name=key+" · "+(number+1).ToString("00");
                int n=r.ReadInt32();
                if(n<1||n>4000000)throw new InvalidDataException("Invalid port mesh "+name);
                var vertices=new Vector3[n];var normals=new Vector3[n];
                for(int j=0;j<n;++j){vertices[j]=V(r);normals[j]=V(r);}
                var mesh=new Mesh{name=name,indexFormat=n>65534?IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.vertices=vertices;mesh.normals=normals;
                int sub=r.ReadInt32();
                mesh.subMeshCount=sub;
                var mat=new Material[sub];
                for(int j=0;j<sub;++j)
                {
                    string finish=Text(r);
                    string path=ctx.assetPath=="Assets/DarkWoods/Game/Resources/PortCuff.tidekit"
                        ? "Assets/DarkWoods/Game/Art/Tideworks/Cuff_"+finish+".mat"
                        : Path.GetDirectoryName(ctx.assetPath).Replace('\\','/')+"/"+finish+".mat";
                    ctx.DependsOnArtifact(path);
                    mat[j]=AssetDatabase.LoadAssetAtPath<Material>(path);
                    if(!mat[j])throw new FileNotFoundException(path);
                    int k=r.ReadInt32();
                    int[] ix=new int[k];
                    Buffer.BlockCopy(r.ReadBytes(k*4),0,ix,0,k*4);
                    mesh.SetTriangles(ix,j,false);
                }
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                ctx.AddObjectToAsset("mesh/"+key+"/"+number,mesh);
                item.AddComponent<MeshFilter>().sharedMesh=mesh;
                item.AddComponent<MeshRenderer>().sharedMaterials=mat;
                int lights=r.ReadInt32();
                for(int k=0;k<lights;++k)
                {
                    var l=new GameObject("检修灯 "+(k+1)).AddComponent<Light>();
                    l.transform.SetParent(item.transform,false);l.transform.localPosition=V(r);
                    var rgb=V(r);l.color=new Color(rgb.x,rgb.y,rgb.z);
                    l.type=LightType.Point;l.shadows=LightShadows.None;
                    l.intensity=r.ReadSingle();l.range=r.ReadSingle();
                }
            }
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException(ctx.assetPath);
            ctx.SetMainObject(root);
        }
    }
}